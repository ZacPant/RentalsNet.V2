function AddReadMore(len) {
    var readMoreTxt = "<i class='fa-solid fa-circle-plus'></i>";
    var readLessTxt = "<i class='fa-solid fa-circle-minus'></i>";

    $(".addReadMore").each(function () {
        var $this = $(this);
        if ($this.find(".firstSec").length) return;

        var allstr = $this.text().trim();
        if (allstr.length > len) {
            var firstSet = allstr.substring(0, len);
            var secdHalf = allstr.substring(len);

            $this.html(`${firstSet}<span class='ellipsis'>...</span><span class='SecSec' style='display:none;'>${secdHalf}</span>
                        <span class='readMore' title='Click to Show More' style='color:grey;font-size:larger;cursor:pointer;'>${readMoreTxt}</span>
                        <span class='readLess' title='Click to Show Less' style='color:grey;font-size:larger;cursor:pointer;display:none;'>${readLessTxt}</span>`);
        }
    });

    $(document).on("click", ".readMore", function () {
        var $parent = $(this).closest(".addReadMore");
        $parent.find(".SecSec, .readLess").slideDown();
        $parent.find(".ellipsis, .readMore").hide();
    });

    $(document).on("click", ".readLess", function () {
        var $parent = $(this).closest(".addReadMore");
        $parent.find(".SecSec, .readLess").slideUp(function () {
            $parent.find(".ellipsis, .readMore").fadeIn();
        });
    });
}
